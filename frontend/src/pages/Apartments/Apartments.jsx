import { useEffect, useState } from "react";
import { Link as RouterLink, useSearchParams } from "react-router-dom";
import { Button } from "@chakra-ui/react";
import { FaPlus } from "react-icons/fa";
import ApartmentFilter from "../../components/apartment/ApartmentFilter";
import ApartmentCard from "../../components/apartment/ApartmentCard";
import ListingLayout from "../../components/ui/ListingLayout";
import useDebounce from "../../hooks/useDebounce";
import { fetchApartments } from "../../services/apartments";
import { isAuthorized } from "../../services/auth";

// Values must match the backend sort keys ("price", not the entity property name).
const SORT_OPTIONS = [
  { value: "id", label: "Newest" },
  { value: "title", label: "Title" },
  { value: "price", label: "Price" },
];

const EMPTY_FILTERS = { countries: [], minPrice: undefined, maxPrice: undefined };

function Apartments() {
  const [searchParams] = useSearchParams();
  const [search, setSearch] = useState(searchParams.get("search") ?? "");
  const [sortItem, setSortItem] = useState("id");
  const [sortOrder, setSortOrder] = useState("desc");
  const [itemsCount, setItemsCount] = useState(12);
  const [filterBy, setFilterBy] = useState(() => {
    const country = searchParams.get("country");
    return country ? { ...EMPTY_FILTERS, countries: [country] } : EMPTY_FILTERS;
  });

  const [apartments, setApartments] = useState([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);

  const debouncedSearch = useDebounce(search);
  // Price inputs also change on every keystroke.
  const debouncedFilter = useDebounce(filterBy);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setLoadError(false);

    // fetchApartments returns undefined when the request failed (it logs the error itself).
    fetchApartments({ search: debouncedSearch, sortItem, sortOrder, itemsCount, ...debouncedFilter })
      .then((response) => {
        if (cancelled) return;
        setApartments(response || []);
        setLoadError(response === undefined);
      })
      .catch(() => !cancelled && setLoadError(true))
      .finally(() => !cancelled && setLoading(false));

    return () => {
      cancelled = true;
    };
  }, [debouncedSearch, sortItem, sortOrder, itemsCount, debouncedFilter, reloadKey]);

  const activeFilters = [
    ...filterBy.countries.map((c) => ({
      key: `country-${c}`,
      label: c,
      onRemove: () => setFilterBy((f) => ({ ...f, countries: f.countries.filter((x) => x !== c) })),
    })),
    ...(filterBy.minPrice !== undefined
      ? [{ key: "min", label: `From $${filterBy.minPrice}`, onRemove: () => setFilterBy((f) => ({ ...f, minPrice: undefined })) }]
      : []),
    ...(filterBy.maxPrice !== undefined
      ? [{ key: "max", label: `Up to $${filterBy.maxPrice}`, onRemove: () => setFilterBy((f) => ({ ...f, maxPrice: undefined })) }]
      : []),
  ];

  const resetFilters = () => {
    setSearch("");
    setFilterBy(EMPTY_FILTERS);
  };

  const visibleApartments = apartments.slice(0, itemsCount);

  return (
    <ListingLayout
      title="Apartments"
      subtitle="Private apartments from hosts. Message the owner directly before you book."
      actions={
        <Button
          as={RouterLink}
          to={isAuthorized() ? "/apartments/create" : "/login"}
          leftIcon={<FaPlus />}
          colorScheme="accent"
        >
          List your apartment
        </Button>
      }
      filters={<ApartmentFilter filter={filterBy} setFilter={setFilterBy} />}
      search={search}
      onSearchChange={setSearch}
      searchPlaceholder="City, country or region"
      sortOptions={SORT_OPTIONS}
      sortItem={sortItem}
      onSortItemChange={setSortItem}
      sortOrder={sortOrder}
      onSortOrderChange={setSortOrder}
      pageSize={itemsCount}
      onPageSizeChange={setItemsCount}
      activeFilters={activeFilters}
      onResetFilters={resetFilters}
      loading={loading}
      loadError={loadError}
      onRetry={() => setReloadKey((k) => k + 1)}
      itemCount={visibleApartments.length}
      emptyTitle="No apartments match your search"
    >
      {visibleApartments.map((apt) => (
        <ApartmentCard
          key={apt.id}
          id={apt.id}
          name={apt.title}
          address={apt.address}
          preview={apt.preview}
          userScore={apt.userScore}
          createdAt={apt.createdAt}
          price={apt.price}
        />
      ))}
    </ListingLayout>
  );
}

export default Apartments;
