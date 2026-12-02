import { useEffect, useState } from "react";
import { Link as RouterLink, Navigate, useLocation, useNavigate } from "react-router-dom";
import {
  Alert,
  AlertIcon,
  Box,
  Button,
  Flex,
  FormControl,
  FormErrorMessage,
  FormHelperText,
  FormLabel,
  Grid,
  Heading,
  HStack,
  Icon,
  Input,
  InputGroup,
  InputLeftAddon,
  InputRightAddon,
  Select,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
  Textarea,
  useToast,
} from "@chakra-ui/react";
import { FaArrowLeft, FaEnvelope, FaInstagram, FaPhone, FaTelegramPlane, FaUser } from "react-icons/fa";
import ImagePicker from "../admin/ImagePicker";
import { COUNTRIES } from "../../constants/countries";
import { fetchApartment, saveApartment } from "../../services/apartments";
import { getCurrentUser, getCurrentUserId, isAuthorized } from "../../services/auth";

const EMPTY = {
  title: "",
  description: "",
  price: "",
  country: "",
  state: "",
  city: "",
  street: "",
  postalCode: "",
  telegram: "",
  instagram: "",
};

const HANDLE_RE = /^@[A-Za-z0-9_.]{2,}$/;

// Same limits as Create/UpdateApartmentCommandValidator + AddressValidator on the backend.
const validate = (v, isEdit, fileCount) => ({
  title: (v.title.trim().length < 3 && "At least 3 characters") || (v.title.length > 100 && "Max 100 characters"),
  description: (!v.description.trim() && "Describe your apartment") || (v.description.length > 500 && "Max 500 characters"),
  price: !(Number(v.price) > 0) && "Enter a price greater than 0",
  country: !v.country && "Choose a country",
  state: (!v.state.trim() && "Enter the region / state") || (v.state.length > 100 && "Max 100 characters"),
  city: (!v.city.trim() && "Enter the city") || (v.city.length > 100 && "Max 100 characters"),
  street: (!v.street.trim() && "Enter the street and building") || (v.street.length > 200 && "Max 200 characters"),
  postalCode: (!v.postalCode.trim() && "Enter the postal code") || (v.postalCode.length > 20 && "Max 20 characters"),
  telegram: v.telegram && !HANDLE_RE.test(v.telegram) && "Use the @username format",
  instagram: v.instagram && !HANDLE_RE.test(v.instagram) && "Use the @username format (not a link)",
  images: !isEdit && fileCount === 0 && "Add at least one photo",
});

function Section({ title, description, children }) {
  return (
    <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 5, md: 7 }}>
      <Heading size="md">{title}</Heading>
      {description && (
        <Text color="gray.500" fontSize="sm" mt={1}>
          {description}
        </Text>
      )}
      <Box mt={5}>{children}</Box>
    </Box>
  );
}

/** Create (no apartmentId) or edit an apartment. Only the owner can edit. */
function ApartmentForm({ apartmentId }) {
  const isEdit = Boolean(apartmentId);
  const navigate = useNavigate();
  const location = useLocation();
  const toast = useToast();
  const user = getCurrentUser();

  const [values, setValues] = useState(EMPTY);
  const [existingImages, setExistingImages] = useState([]);
  const [files, setFiles] = useState([]);
  const [touched, setTouched] = useState({});
  const [loading, setLoading] = useState(isEdit);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!isEdit || !isAuthorized()) return;
    fetchApartment(apartmentId).then((data) => {
      if (!data) {
        setError("This apartment doesn't exist.");
        setLoading(false);
        return;
      }
      if (data.ownerId !== getCurrentUserId()) {
        navigate(`/apartments/${apartmentId}`, { replace: true });
        return;
      }
      let a = {};
      try {
        a = JSON.parse(data.jsonAddress || "{}");
      } catch {
        a = {};
      }
      setValues({
        title: data.title ?? "",
        description: data.description ?? "",
        price: String(data.price ?? ""),
        country: a.Country ?? "",
        state: a.State ?? "",
        city: a.City ?? "",
        street: a.Street ?? "",
        postalCode: a.PostalCode ?? "",
        telegram: data.telegram ?? "",
        instagram: data.instagram ?? "",
      });
      setExistingImages((data.images ?? []).filter(Boolean));
      // Saved values that break today's rules (e.g. an Instagram link) are shown right away.
      setTouched({ telegram: true, instagram: true });
      setLoading(false);
    });
  }, [isEdit, apartmentId, navigate]);

  if (!isAuthorized()) return <Navigate to="/login" replace state={{ from: location.pathname }} />;

  const errors = validate(values, isEdit, files.length);
  const hasErrors = Object.values(errors).some(Boolean);
  const invalid = (name) => Boolean(touched[name] && errors[name]);
  const field = (name) => ({
    value: values[name],
    onChange: (e) => setValues((v) => ({ ...v, [name]: e.target.value })),
    onBlur: () => setTouched((t) => ({ ...t, [name]: true })),
  });
  const countries = values.country && !COUNTRIES.includes(values.country) ? [values.country, ...COUNTRIES] : COUNTRIES;

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (hasErrors) {
      setTouched(Object.fromEntries(Object.keys(errors).map((k) => [k, true])));
      setError("Some fields need attention.");
      return;
    }

    // CreateApartmentForm uses PriceForNight, UpdateApartmentForm uses Price.
    const data = new FormData();
    data.append("Title", values.title.trim());
    data.append("Description", values.description.trim());
    data.append(isEdit ? "Price" : "PriceForNight", values.price);
    data.append("Country", values.country);
    data.append("State", values.state.trim());
    data.append("City", values.city.trim());
    data.append("Street", values.street.trim());
    data.append("PostalCode", values.postalCode.trim());
    if (values.telegram) data.append("Telegram", values.telegram.trim());
    if (values.instagram) data.append("Instagram", values.instagram.trim());
    files.forEach((f) => data.append("Images", f));

    setSaving(true);
    setError("");
    const result = await saveApartment(apartmentId, data);
    setSaving(false);

    if (!result.ok) {
      setError(result.message);
      return;
    }
    toast({ title: isEdit ? "Apartment updated" : "Apartment listed", status: "success", duration: 3000 });
    navigate(isEdit ? `/apartments/${apartmentId}` : "/profile?tab=apartments");
  };

  if (loading) {
    return (
      <Box maxW="5xl" mx="auto" px={{ base: 4, md: 8 }} py={10}>
        <Skeleton h="40px" w="300px" mb={6} />
        <Skeleton h="400px" borderRadius="card" />
      </Box>
    );
  }

  return (
    <Box maxW="5xl" mx="auto" px={{ base: 4, md: 8 }} py={{ base: 6, md: 10 }}>
      <Button
        as={RouterLink}
        to={isEdit ? `/apartments/${apartmentId}` : "/apartments"}
        variant="ghost"
        size="sm"
        leftIcon={<FaArrowLeft />}
        ml={-3}
        mb={3}
      >
        {isEdit ? "Back to the apartment" : "All apartments"}
      </Button>
      <Heading size="xl">{isEdit ? "Edit your apartment" : "List your apartment"}</Heading>
      <Text color="gray.500" mt={1} mb={8}>
        {isEdit ? "Changes are visible to guests right after saving." : "Free to list. Guests contact you via the built-in chat."}
      </Text>

      <Grid
        as="form"
        onSubmit={handleSubmit}
        noValidate
        templateColumns={{ base: "minmax(0, 1fr)", lg: "minmax(0, 2fr) minmax(0, 1fr)" }}
        gap={8}
        alignItems="start"
      >
        <Stack spacing={6} minW={0}>
          <Section title="Basics" description="What guests see first in the list.">
            <Stack spacing={5}>
              <FormControl isRequired isInvalid={invalid("title")}>
                <FormLabel fontSize="sm">Title</FormLabel>
                <Input {...field("title")} maxLength={100} placeholder="e.g. Cozy flat near the old town" autoFocus={!isEdit} />
                <FormErrorMessage>{errors.title}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("description")}>
                <FormLabel fontSize="sm">Description</FormLabel>
                <Textarea {...field("description")} rows={5} maxLength={500} placeholder="Rooms, beds, view, what's nearby…" />
                <FormHelperText textAlign="right">{values.description.length} / 500</FormHelperText>
                <FormErrorMessage>{errors.description}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("price")} maxW={{ sm: "260px" }}>
                <FormLabel fontSize="sm">Price per night</FormLabel>
                <InputGroup>
                  <InputLeftAddon>$</InputLeftAddon>
                  <Input {...field("price")} type="number" min={1} step="0.01" />
                  <InputRightAddon>/ night</InputRightAddon>
                </InputGroup>
                <FormErrorMessage>{errors.price}</FormErrorMessage>
              </FormControl>
            </Stack>
          </Section>

          <Section title="Address" description="Shown on the apartment page.">
            <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
              <FormControl isRequired isInvalid={invalid("country")}>
                <FormLabel fontSize="sm">Country</FormLabel>
                <Select {...field("country")} placeholder="Choose a country">
                  {countries.map((c) => (
                    <option key={c} value={c}>
                      {c}
                    </option>
                  ))}
                </Select>
                <FormErrorMessage>{errors.country}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("state")}>
                <FormLabel fontSize="sm">Region / state</FormLabel>
                <Input {...field("state")} maxLength={100} />
                <FormErrorMessage>{errors.state}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("city")}>
                <FormLabel fontSize="sm">City</FormLabel>
                <Input {...field("city")} maxLength={100} />
                <FormErrorMessage>{errors.city}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={invalid("postalCode")}>
                <FormLabel fontSize="sm">Postal code</FormLabel>
                <Input {...field("postalCode")} maxLength={20} />
                <FormErrorMessage>{errors.postalCode}</FormErrorMessage>
              </FormControl>
            </SimpleGrid>
            <FormControl isRequired isInvalid={invalid("street")} mt={4}>
              <FormLabel fontSize="sm">Street and building</FormLabel>
              <Input {...field("street")} maxLength={200} />
              <FormErrorMessage>{errors.street}</FormErrorMessage>
            </FormControl>
          </Section>

          <Section title="Photos" description="Bright, wide photos get more guests. The first photo is the cover.">
            <FormControl isRequired={!isEdit} isInvalid={invalid("images")}>
              <ImagePicker files={files} onChange={setFiles} existing={existingImages} isInvalid={invalid("images")} />
              <FormErrorMessage>{errors.images}</FormErrorMessage>
            </FormControl>
          </Section>
        </Stack>

        {/* Contacts + save */}
        <Stack spacing={6} position={{ lg: "sticky" }} top="88px">
          <Section title="Contacts" description="From your profile. Change them on the profile page.">
            <Stack spacing={3} fontSize="sm">
              {[
                [FaUser, `${user?.firstName ?? ""} ${user?.lastName ?? ""}`.trim()],
                [FaEnvelope, user?.email],
                [FaPhone, user?.phoneNumber],
              ].map(([icon, value], i) => (
                <HStack key={i} spacing={3}>
                  <Icon as={icon} color="brand.400" />
                  <Text color={value ? "gray.700" : "gray.400"}>{value || "not set"}</Text>
                </HStack>
              ))}
            </Stack>
            <Stack spacing={4} mt={5}>
              <FormControl isInvalid={invalid("telegram")}>
                <FormLabel fontSize="sm">Telegram (optional)</FormLabel>
                <InputGroup>
                  <InputLeftAddon>
                    <FaTelegramPlane />
                  </InputLeftAddon>
                  <Input {...field("telegram")} placeholder="@username" />
                </InputGroup>
                <FormErrorMessage>{errors.telegram}</FormErrorMessage>
              </FormControl>
              <FormControl isInvalid={invalid("instagram")}>
                <FormLabel fontSize="sm">Instagram (optional)</FormLabel>
                <InputGroup>
                  <InputLeftAddon>
                    <FaInstagram />
                  </InputLeftAddon>
                  <Input {...field("instagram")} placeholder="@username" />
                </InputGroup>
                <FormErrorMessage>{errors.instagram}</FormErrorMessage>
              </FormControl>
            </Stack>
          </Section>

          <Box bg="white" borderRadius="card" boxShadow="card" p={5}>
            {error && (
              <Alert status="error" borderRadius="md" mb={4} fontSize="sm">
                <AlertIcon />
                {error}
              </Alert>
            )}
            <Button type="submit" size="lg" w="full" colorScheme="accent" isLoading={saving} loadingText={files.length ? "Uploading photos…" : "Saving…"}>
              {isEdit ? "Save changes" : "Publish apartment"}
            </Button>
            <Flex justify="center" mt={2}>
              <Button as={RouterLink} to={isEdit ? `/apartments/${apartmentId}` : "/apartments"} variant="link" size="sm">
                Cancel
              </Button>
            </Flex>
          </Box>
        </Stack>
      </Grid>
    </Box>
  );
}

export default ApartmentForm;
