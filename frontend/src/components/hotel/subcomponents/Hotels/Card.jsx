import PropertyCard from "../../../ui/PropertyCard";

function Card({ id, name, preview, rating, address, userScore }) {
  return (
    <PropertyCard
      to={`/hotels/${id}`}
      image={preview}
      title={name}
      location={address}
      userScore={userScore}
      stars={rating}
      meta="See rooms & prices"
    />
  );
}

export default Card;
